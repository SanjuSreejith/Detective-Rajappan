import sys

def check_braces(filename):
    with open(filename, 'r', encoding='utf-8') as f:
        lines = f.readlines()

    stack = []
    
    for line_num, line in enumerate(lines, 1):
        # Ignore comments and strings for better accuracy
        clean_line = line.split('//')[0]
        for char_pos, char in enumerate(clean_line):
            if char == '{':
                stack.append((line_num, char_pos))
            elif char == '}':
                if len(stack) == 0:
                    print(f"Extra closing brace found at line {line_num} (Stack already empty!)")
                    return
                stack.pop()
                if len(stack) == 0:
                    print(f"Global level reached (Class closed) at line {line_num}")

if __name__ == '__main__':
    check_braces(sys.argv[1])
